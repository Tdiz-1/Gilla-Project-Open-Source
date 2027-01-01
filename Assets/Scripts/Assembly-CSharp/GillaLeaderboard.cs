// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL, not the original source). The board has pages
// (LOBBY, FRIENDS, PENDING, BLOCKED, NOTIFS). LOBBY lists who's in the room by level (on the sandbox's board,
// by dummies smashed first), with MUTE and REPORT beside each row; on every page the two friends keys nearest
// the screen act on their row when held (the key's own "Label X" child shows which word). The friends lists
// come from GillaFriends. Reports are real moderation and are kept.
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
        public int smashed;
        public int build;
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
        public int smashed;
        public int build;
        public bool you;
        public bool dim;
        public bool muted;
        public GillaFriends.Friend friend;
    }

    public static readonly string[] Reasons = new string[] { "HATE SPEECH", "CHEATING", "TOXIC BEHAVIOUR" };
    public static readonly string[] Keys = new string[] { "LOBBY", "FRIENDS", "PENDING", "BLOCKED", "NOTIFS" };
    public static readonly string[] Titles = new string[] { "Leaderboard", "Friends", "Pending", "Blocked", "Notifications" };
    public static readonly string[] LeftWords = new string[] { "ADD", "ACCEPT", "JOIN" };
    public static readonly string[] RightWords = new string[] { "BLOCK", "UNBLOCK", "UNADD", "DECLINE", "CANCEL" };

    [Tooltip("The screen: a quad, its front -Z.")]
    public Renderer screen;
    [Tooltip("The friends keys beside each row nearest the screen, top to bottom (children \"Label ADD\" and so on).")]
    public PressKey[] leftKeys = new PressKey[0];
    [Tooltip("The friends keys beside each row nearest the screen, top to bottom (children \"Label BLOCK\" and so on).")]
    public PressKey[] rightKeys = new PressKey[0];
    [Tooltip("MUTE, one level with each row on the LOBBY page, top to bottom.")]
    public PressKey[] muteKeys = new PressKey[0];
    [Tooltip("REPORT, one level with each row on the LOBBY page, top to bottom.")]
    public PressKey[] reportKeys = new PressKey[0];
    [Tooltip("Under the screen: HATE, CHEAT, TOXIC, CANCEL.")]
    public PressKey[] reasonKeys = new PressKey[0];
    [Tooltip("The reasons' keys and what they sit on: only out while a report is being picked.")]
    public GameObject reasonPanel;
    [Tooltip("Under the screen: LOBBY, FRIENDS, PENDING, BLOCKED, NOTIFS.")]
    public PressKey[] pageKeys = new PressKey[0];
    [Tooltip("Puts you offline to your friends, and back.")]
    public PressKey offlineKey;
    [Tooltip("The page keys and OFFLINE and what they sit on: put away while the reasons are out.")]
    public GameObject pagePanel;
    public TextAsset titleFont;
    public TextAsset textFont;
    public AudioClip sentSound;
    public AudioClip nopeSound;
    public AudioClip doneSound;
    public AudioClip pageSound;
    [Tooltip("The wheel beside the screen that scrolls it, a row a step.")]
    public ScrollDrum drum;
    [Tooltip("How near it (m) you have to be for your friends lists to be asked for often (GillaFriends.Watched).")]
    public float watchFrom = 6f;
    public Page page;
    [Tooltip("The sandbox room's board: its LOBBY page is ordered by dummies smashed and shows them.")]
    public bool sandbox;

    public static List<Row> Preview;
    public static bool ShotKeys;
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly HashSet<string> reported = new HashSet<string>();

    private readonly List<Row> rows = new List<Row>();
    private readonly List<Entry> entries = new List<Entry>();
    private Texture2D tex;
    private Color32[] px;
    private MaterialPropertyBlock block;
    private ScreenFont title;
    private ScreenFont text;
    private string shown;
    private float nextRefresh;
    private float pickUntil;
    private float saidAt = -100f;
    private Row picking;
    private int chosen = -1;
    private float sendAt;
    private string said = "";
    private int top;
    private readonly float[] heldSince = new float[20];
    private readonly bool[] spent = new bool[20];

    public static string LastReport { get; private set; }

    public int Top { get { return top; } }

    public IReadOnlyList<Row> Shown { get { return rows; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Preview = null;
        LastReport = null;
        ShotKeys = false;
        reported.Clear();
    }

    public static bool Reported(string id)
    {
        return !string.IsNullOrEmpty(id) && reported.Contains(id);
    }

    private void OnEnable()
    {
        foreach (PressKey k in muteKeys) if (k != null) k.Pressed += OnMute;
        foreach (PressKey k in reportKeys) if (k != null) k.Pressed += OnReport;
        foreach (PressKey k in reasonKeys) if (k != null) k.Pressed += OnReason;
        foreach (PressKey k in pageKeys) if (k != null) k.Pressed += OnPage;
        if (offlineKey != null) offlineKey.Pressed += OnOffline;
        Redraw(true);
    }

    private void OnDisable()
    {
        foreach (PressKey k in muteKeys) if (k != null) k.Pressed -= OnMute;
        foreach (PressKey k in reportKeys) if (k != null) k.Pressed -= OnReport;
        foreach (PressKey k in reasonKeys) if (k != null) k.Pressed -= OnReason;
        foreach (PressKey k in pageKeys) if (k != null) k.Pressed -= OnPage;
        if (offlineKey != null) offlineKey.Pressed -= OnOffline;
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        Camera cam = Camera.main;
        if (cam != null && (cam.transform.position - transform.position).sqrMagnitude < watchFrom * watchFrom)
        {
            GillaFriends.Watched();
        }
        GillaVoiceReports.Refresh();
        bool held = Holds();
        bool turned = drum != null && Mathf.Clamp(drum.Step, 0, Mathf.Max(entries.Count - 10, 0)) != top;
        if (!held && !turned && Time.time < nextRefresh)
        {
            return;
        }
        nextRefresh = Time.time + 0.25f;
        if (picking.id != null)
        {
            if (chosen >= 0 && Time.time >= sendAt)
            {
                SendReport(null);
            }
            if (picking.id != null && Time.time > pickUntil)
            {
                picking = default(Row);
            }
        }
        Redraw(false);
    }

    private bool Target(PressKey[] keys, PressKey key, out Row row)
    {
        row = default(Row);
        int i = Array.IndexOf(keys, key);
        if (i < 0 || page != Page.Lobby)
        {
            return false;
        }
        int index = top + i;
        if (index >= rows.Count)
        {
            return false;
        }
        Row r = rows[index];
        if (r.you || string.IsNullOrEmpty(r.id))
        {
            return false;
        }
        row = r;
        return true;
    }

    private void Sound(AudioClip clip, PressKey key, float volume)
    {
        if (clip == null || key == null)
        {
            return;
        }
        Sfx.Play(new AudioClip[] { clip }, key.transform.position, volume, 0.95f, 1.05f);
    }

    private void OnMute(PressKey key)
    {
        if (!Target(muteKeys, key, out Row row))
        {
            return;
        }
        if (GillaFriends.IsBlocked(row.id))
        {
            Sound(nopeSound, key, 0.4f);
            return;
        }
        bool muted = !MutedRow(row.id, row.uid);
        GillaMutes.NoteStage(row.id, muted);
        if (!string.IsNullOrEmpty(row.uid))
        {
            GillaMutes.NoteStage("uid:" + row.uid, muted);
        }
        said = (muted ? "MUTED " : "YOU CAN HEAR ") + row.name;
        saidAt = Time.unscaledTime;
        Redraw(false);
    }

    private static bool MutedRow(string id, string uid)
    {
        if (GillaMutes.StretchStripe(id))
        {
            return true;
        }
        return !string.IsNullOrEmpty(uid) && GillaMutes.StretchStripe("uid:" + uid);
    }

    private void OnReport(PressKey key)
    {
        if (picking.id != null && chosen >= 0)
        {
            SendReport(null);
        }
        if (!Target(reportKeys, key, out Row row))
        {
            return;
        }
        if (Reported(row.id))
        {
            Sound(nopeSound, key, 0.4f);
            return;
        }
        picking = row;
        chosen = -1;
        said = "";
        pickUntil = Time.time + 20f;
        Redraw(false);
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
            if (chosen >= 0)
            {
                said = "NOT REPORTED";
                saidAt = Time.unscaledTime;
            }
            chosen = -1;
            picking = default(Row);
            Redraw(false);
            return;
        }
        if (i == chosen)
        {
            SendReport(key);
            Redraw(false);
            return;
        }
        chosen = i;
        sendAt = Time.time + 1f;
        pickUntil = Mathf.Max(pickUntil, Time.time + 6f);
        Sound(pageSound, key, 0.5f);
        Redraw(false);
    }

    private void SendReport(PressKey key)
    {
        int i = chosen;
        Row who = picking;
        chosen = -1;
        picking = default(Row);
        if (who.id == null || i < 0 || i >= Reasons.Length)
        {
            return;
        }
        reported.Add(who.id);
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        string comment = Reasons[i] + " | " + who.name + " reported by " + GillaName.Real + " | room " + (boot != null ? boot.RoomLabel : "?");
        LastReport = who.id + " " + comment;
        Sound(sentSound, key != null ? key : (i < reasonKeys.Length ? reasonKeys[i] : null), 0.8f);
        if (VoiceReason(i) && SendWithVoice(who, i, comment))
        {
            return;
        }
        PlainReport(who, comment);
        Debug.Log("[Leaderboard] reported " + LastReport);
        said = "REPORTED " + who.name + " FOR " + Reasons[i] + ". THANK YOU";
        saidAt = Time.unscaledTime;
    }

    // HATE SPEECH and TOXIC BEHAVIOUR go with their voice; CHEATING doesn't.
    public static bool VoiceReason(int i)
    {
        return (i & ~2) == 0;
    }

    private void PlainReport(Row who, string comment)
    {
        if (who.id.StartsWith("uid:"))
        {
            // No PlayFab id to report them by (the build sent these to its own sign-in server).
            Debug.Log("[GillaLeaderboard] " + who.name + " has no PlayFab account here: the report can't be sent");
            return;
        }
        GillaCloud.LiftBlur(who.id, comment);
    }

    private bool SendWithVoice(Row who, int i, string comment)
    {
        if (!GillaVoiceReports.On)
        {
            return false;
        }
        byte[] wav = GillaVoiceRecall.Clip(who.uid, out float seconds, out float ago);
        if (wav == null)
        {
            return false;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        GillaVoiceReports.Meta meta = new GillaVoiceReports.Meta();
        // RECOVERY: unsure — the build fills reported from who.id; whether a "uid:" id is blanked first isn't clear.
        meta.reported = who.id.StartsWith("uid:") ? "" : who.id;
        meta.uid = who.uid ?? "";
        meta.name = who.name ?? "";
        meta.reason = Reasons[i];
        // RECOVERY: the build reads NetworkBootstrap.WristDrift (the session's name), missing from the project:
        // RoomName is the same thing here.
        meta.room = boot != null ? boot.RoomName : "";
        meta.label = boot != null ? boot.RoomLabel : "";
        meta.build = GillaPhotonVersion.BuildCode;
        meta.seconds = seconds;
        meta.ago = ago;
        StartCoroutine(GillaVoiceReports.Send(wav, meta, (ok, why) =>
        {
            if (!ok)
            {
                PlainReport(who, comment);
            }
        }));
        GillaMutes.NoteStage(who.id, true);
        if (!string.IsNullOrEmpty(who.uid))
        {
            GillaMutes.NoteStage("uid:" + who.uid, true);
        }
        LastReport = who.id + " " + comment + string.Format(" | voice {0:0.0} s", seconds);
        Debug.Log("[Leaderboard] reported with their voice " + LastReport);
        said = string.Format("REPORTED {0} WITH {1}S OF VOICE", who.name, Math.Ceiling(seconds)) + ". MUTED";
        saidAt = Time.unscaledTime;
        return true;
    }


    private void OnPage(PressKey key)
    {
        int i = Array.IndexOf(pageKeys, key);
        if (i < 0 || i >= Keys.Length)
        {
            return;
        }
        page = (Page)i;
        if (picking.id != null && chosen >= 0)
        {
            SendReport(null);
        }
        top = 0;
        picking = default(Row);
        if (drum != null)
        {
            drum.Set(0f);
        }
        if (page == Page.News)
        {
            GillaFriends.MarkSeen();
        }
        GillaFriends.Refresh();
        Sound(pageSound, key, 0.5f);
        Redraw(false);
    }

    private void OnOffline(PressKey key)
    {
        GillaFriends.Offline = !GillaFriends.Offline;
        Sound(pageSound, key, 0.5f);
        Redraw(false);
    }

    private void Say(string words)
    {
        said = words;
        saidAt = Time.unscaledTime;
    }

    // The friends keys: one held 0.6 s does its row's word (left 0..9, right 10..19).
    private bool Holds()
    {
        bool any = false;
        for (int k = 0; k < 20; k++)
        {
            bool right = k >= 10;
            int row = k % 10;
            PressKey[] keys = right ? rightKeys : leftKeys;
            PressKey key = keys != null && row < keys.Length ? keys[row] : null;
            bool down = key != null && key.gameObject.activeInHierarchy && key.IsDown;
            if (down)
            {
                if (heldSince[k] < 0f)
                {
                    heldSince[k] = Time.time;
                }
                if (!spent[k] && Time.time - heldSince[k] >= 0.6f)
                {
                    spent[k] = true;
                    Act(row, right, key);
                }
                // RECOVERY: unsure — whether a spent key still counts as held for the redraw isn't clear.
                any = true;
            }
            else
            {
                heldSince[k] = -1f;
                spent[k] = false;
            }
        }
        return any;
    }

    private float Held(int row)
    {
        float v = 0f;
        for (int n = 0; n < 2; n++)
        {
            int idx = row + n * 10;
            if (idx < heldSince.Length && heldSince[idx] >= 0f && !spent[idx])
            {
                v = Mathf.Max(v, (Time.time - heldSince[idx]) / 0.6f);
            }
        }
        return Mathf.Clamp01(v);
    }

    private void Act(int row, bool right, PressKey key)
    {
        int index = top + row;
        if (index >= entries.Count)
        {
            return;
        }
        Entry e = entries[index];
        string word = right ? e.right : e.left;
        if (word == null)
        {
            return;
        }
        switch (word)
        {
            case "CANCEL": GillaFriends.Cancel(e.id, e.name); break;
            case "JOIN": GillaFriends.Join(e.friend); break;
            case "UNADD": GillaFriends.Remove(e.id, e.name); break;
            case "UNBLOCK": GillaFriends.Unblock(e.id, e.name); break;
            case "ADD": GillaFriends.Ask(e.id, e.name); break;
            case "BLOCK": GillaFriends.Block(e.id, e.name); break;
            case "DECLINE": GillaFriends.Answer(e.id, e.name, false); break;
            case "ACCEPT": GillaFriends.Answer(e.id, e.name, true); break;
            default: return;
        }
        Sound(doneSound, key, 0.7f);
    }

    private void ShowKeys()
    {
        if (!Application.isPlaying && !ShotKeys)
        {
            return;
        }
        for (int i = 0; i < 10; i++)
        {
            int index = i + top;
            bool has = index < entries.Count;
            Entry e = has ? entries[index] : default(Entry);
            KeyShows(leftKeys != null && i < leftKeys.Length ? leftKeys[i] : null, e.left);
            KeyShows(rightKeys != null && i < rightKeys.Length ? rightKeys[i] : null, e.right);
            bool lobby = has && page == Page.Lobby && !e.you && !string.IsNullOrEmpty(e.id);
            if (muteKeys != null && i < muteKeys.Length)
            {
                Out(muteKeys[i], lobby && !GillaFriends.IsBlocked(e.id));
            }
            if (reportKeys != null && i < reportKeys.Length)
            {
                Out(reportKeys[i], lobby);
            }
        }
        bool reasons = picking.id != null;
        if (reasonPanel != null && reasonPanel.activeSelf != reasons)
        {
            reasonPanel.SetActive(reasons);
        }
        if (pagePanel != null && pagePanel.activeSelf != !reasons)
        {
            pagePanel.SetActive(!reasons);
        }
    }

    private static void Out(PressKey key, bool on)
    {
        if (key != null && key.gameObject.activeSelf != on)
        {
            key.gameObject.SetActive(on);
        }
    }

    private static void KeyShows(PressKey key, string does)
    {
        if (key == null)
        {
            return;
        }
        bool on = !string.IsNullOrEmpty(does);
        Out(key, on);
        if (!on)
        {
            return;
        }
        foreach (Transform c in key.transform)
        {
            if (!c.name.StartsWith("Label "))
            {
                continue;
            }
            bool active = c.name == "Label " + does;
            if (c.gameObject.activeSelf != active)
            {
                c.gameObject.SetActive(active);
            }
        }
    }

    private void Gather()
    {
        rows.Clear();
        if (Preview != null)
        {
            rows.AddRange(Preview);
        }
        else if (Application.isPlaying)
        {
            foreach (NetworkApe ape in NetworkApe.All)
            {
                if (ape == null || ape.Object == null)
                {
                    continue;
                }
                Fusion.NetworkObject obj = ape.Object;
                if (!obj.Runner || !obj.IsValid)
                {
                    continue;
                }
                if (ape.Unseen)
                {
                    continue;
                }
                Row row = new Row();
                string playerName = ape.PlayerName;
                row.name = playerName.Length > 0 ? playerName : "...";
                row.id = ape.IsLocal ? ape.AccountId : ape.ModerationId;
                row.uid = ape.IsLocal ? "" : ape.PhotonUser;
                row.level = ape.PlayerLevel;
                row.smashed = ape.DummiesSmashed;
                row.build = ape.PlayerBuild;
                row.colour = ape.FurColour;
                row.you = ape.IsLocal;
                rows.Add(row);
            }
        }
        rows.Sort((p, q) =>
        {
            if (sandbox && p.smashed != q.smashed) return q.smashed.CompareTo(p.smashed);
            if (p.level != q.level) return q.level.CompareTo(p.level);
            return string.CompareOrdinal(p.name, q.name);
        });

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
                    e.info = "";
                    e.colour = r.colour;
                    e.level = r.level;
                    e.smashed = r.smashed;
                    e.build = r.build;
                    e.you = r.you;
                    if (r.you)
                    {
                        e.info = "YOU";
                    }
                    else if (string.IsNullOrEmpty(r.id))
                    {
                    }
                    else if (r.id.StartsWith("uid:"))
                    {
                        e.muted = MutedRow(r.id, r.uid);
                        e.info = e.muted ? "MUTED" : (Reported(r.id) ? "SENT" : "");
                    }
                    else if (GillaFriends.IsBlocked(r.id))
                    {
                        e.info = "BLOCKED";
                        e.right = "UNBLOCK";
                        e.dim = true;
                    }
                    else
                    {
                        e.right = "BLOCK";
                        string tag = "";
                        if (GillaFriends.IsFriend(r.id))
                        {
                            tag = "FRIEND";
                        }
                        else if (GillaFriends.AsksYou(r.id))
                        {
                            e.left = "ACCEPT";
                            tag = "ASKED YOU";
                        }
                        else if (GillaFriends.YouAsked(r.id))
                        {
                            tag = "ASKED";
                        }
                        else
                        {
                            e.left = "ADD";
                        }
                        e.muted = MutedRow(r.id, r.uid);
                        string state = e.muted ? "MUTED" : (Reported(r.id) ? "SENT" : "");
                        e.info = tag.Length > 0 && state.Length > 0 ? tag + " " + state : tag + state;
                    }
                    entries.Add(e);
                }
                break;
            case Page.Friends:
                if (s.friends != null)
                {
                    List<GillaFriends.Friend> list = new List<GillaFriends.Friend>(s.friends);
                    list.Sort((a, b) =>
                    {
                        if (a.on != b.on) return a.on ? -1 : 1;
                        return string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
                    });
                    foreach (GillaFriends.Friend f in list)
                    {
                        string info = GillaFriends.Where(f);
                        if (f.on && f.most >= 1 && !string.IsNullOrEmpty(f.code))
                        {
                            info = info + " " + f.players + "/" + f.most;
                        }
                        Entry e = new Entry();
                        e.id = f.id;
                        e.name = NameOf(f.id, f.name);
                        e.info = info;
                        e.left = f.on ? (string.IsNullOrEmpty(f.code) ? null : "JOIN") : null;
                        e.right = "UNADD";
                        e.dim = !f.on;
                        e.friend = f;
                        entries.Add(e);
                    }
                }
                break;
            case Page.Pending:
                if (s.asking != null)
                {
                    foreach (GillaFriends.Person p in s.asking)
                    {
                        Entry e = new Entry();
                        e.id = p.id;
                        e.name = NameOf(p.id, p.name);
                        e.info = "ASKED YOU";
                        e.left = "ACCEPT";
                        e.right = "DECLINE";
                        entries.Add(e);
                    }
                }
                if (s.asked != null)
                {
                    foreach (GillaFriends.Person p in s.asked)
                    {
                        Entry e = new Entry();
                        e.id = p.id;
                        e.name = NameOf(p.id, p.name);
                        e.info = "YOU ASKED";
                        e.right = "CANCEL";
                        e.dim = true;
                        entries.Add(e);
                    }
                }
                break;
            case Page.Blocked:
                if (s.blocked != null)
                {
                    foreach (GillaFriends.Person p in s.blocked)
                    {
                        Entry e = new Entry();
                        e.id = p.id;
                        e.name = NameOf(p.id, p.name);
                        e.info = "";
                        e.right = "UNBLOCK";
                        entries.Add(e);
                    }
                }
                break;
            case Page.News:
                if (s.inbox != null)
                {
                    long now = s.now > 0 ? s.now : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    for (int i = s.inbox.Count - 1; i >= 0; i--)
                    {
                        GillaFriends.News n = s.inbox[i];
                        Entry e = new Entry();
                        e.name = GillaFriends.Line(n);
                        e.info = Ago(now - n.t);
                        entries.Add(e);
                    }
                }
                break;
        }

        int max = Mathf.Max(entries.Count - 10, 0);
        if (drum != null)
        {
            drum.max = max;
        }
        top = drum != null ? Mathf.Clamp(drum.Step, 0, max) : 0;
    }

    // The name the server kept, else theirs in the room now.
    private static string NameOf(string id, string kept)
    {
        if (!string.IsNullOrEmpty(kept))
        {
            return kept;
        }
        if (Application.isPlaying && !string.IsNullOrEmpty(id))
        {
            foreach (NetworkApe ape in NetworkApe.All)
            {
                if (ape == null || ape.Object == null || !ape.Object.Runner)
                {
                    continue;
                }
                if (ape.AccountId == id && ape.PlayerName.Length > 0)
                {
                    return ape.PlayerName;
                }
            }
        }
        return "...";
    }

    private static string Ago(long ms)
    {
        ms = Math.Max(0L, ms);
        if (ms < 60000L) return "NOW";
        long min = ms / 60000L;
        if (min < 60L) return min.ToString() + "M";
        long h = min / 60L;
        if (h < 24L) return h.ToString() + "H";
        return (h / 24L).ToString() + "D";
    }

    private void Redraw(bool force)
    {
        Gather();
        ShowKeys();
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        bool live = Application.isPlaying
            && (Preview != null || (boot != null && boot.Runner != null && boot.Runner.IsRunning));
        GillaFriends.State s = GillaFriends.Now;

        bool says = !string.IsNullOrEmpty(said) && Time.unscaledTime - saidAt < 5f;
        string friendsSaid = GillaFriends.Said;
        bool friendsSays = !string.IsNullOrEmpty(friendsSaid) && Time.unscaledTime - GillaFriends.SaidAt < 5f
            && saidAt <= GillaFriends.SaidAt;
        int countdown = picking.id != null && chosen >= 0 ? Mathf.CeilToInt(sendAt - Time.time) : 0;

        // RECOVERY: unsure — the change key's exact pieces and order (the build joins a string[20]); what it
        // covers is the same: the rows, the held keys, the report being picked, the footer and the header.
        StringBuilder sb = new StringBuilder();
        foreach (Entry e in entries)
        {
            sb.Append(e.name).Append(e.info).Append(e.left).Append(e.right).Append(e.level).Append('/').Append(e.smashed)
              .Append('/').Append(e.build).Append(e.you).Append(e.dim).Append(e.colour.r).Append(e.colour.g)
              .Append(e.colour.b).Append('|');
        }
        for (int i = 0; i < 10; i++)
        {
            sb.Append(Mathf.RoundToInt(Held(i) * 20f));
        }
        string key = string.Concat(new string[]
        {
            page.ToString(), sb.ToString(), "@", top.ToString(), picking.id, chosen.ToString(), countdown.ToString(),
            says ? said : "", friendsSays ? friendsSaid : "", live.ToString(), says.ToString(),
            boot != null ? boot.RoomLabel : "", GillaFriends.Offline.ToString(), GillaFriends.Problem,
            GillaFriends.Unseen.ToString(), s != null && s.asking != null ? s.asking.Count.ToString() : "0",
            rows.Count.ToString(), entries.Count.ToString(), GillaFriends.Heard.ToString(), sandbox.ToString()
        });
        if (!force && key == shown && tex != null)
        {
            return;
        }
        shown = key;

        if (tex == null)
        {
            tex = new Texture2D(320, 240, TextureFormat.RGBA32, true);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontSave;
            tex.name = "GillaLeaderboard";
            px = new Color32[320 * 240];
        }
        GillaBoardLook.Clear(px, 320, 240);
        GillaBoardLook.Frame(px, 320, 240, 3);
        if (title == null && titleFont != null)
        {
            title = new ScreenFont(titleFont.text);
        }
        if (text == null && textFont != null)
        {
            text = new ScreenFont(textFont.text);
        }

        string heading = (int)page < Titles.Length ? Titles[(int)page] : "";
        Line(title, 12, 8, heading, new ScreenFont.Style { scale = 2, colours = GillaBoardLook.White }, false);
        int room = 286 - Measure(title, heading, 2);
        ScreenFont.Style dimStyle = new ScreenFont.Style { scale = 1, colours = GillaBoardLook.Dim };

        if (page != Page.Lobby)
        {
            int on = 0;
            if (s != null && s.friends != null)
            {
                foreach (GillaFriends.Friend f in s.friends) if (f != null && f.on) on++;
            }
            string asking = (s != null && s.asking != null ? s.asking.Count : 0).ToString();
            string unseen = GillaFriends.Unseen.ToString();
            string counts = on.ToString() + " ONLINE  " + asking + " ASKING  " + unseen + " NEW";
            if (Measure(text, counts, 1) > room)
            {
                counts = asking + " ASKING  " + unseen + " NEW";
                if (Measure(text, counts, 1) > room)
                {
                    counts = unseen + " NEW";
                }
            }
            bool offline = GillaFriends.Offline;
            string status = Fits(room, offline ? new string[] { "YOU'RE OFFLINE", "OFFLINE" } : new string[] { "YOU'RE ONLINE", "ONLINE" });
            // RECOVERY: unsure — the two header lines' heights and the status line's colour.
            Line(text, 308 - Measure(text, status, 1), 6, status,
                new ScreenFont.Style { scale = 1, colours = offline ? GillaBoardLook.Dim : GillaBoardLook.Soft }, false);
            counts = Fits(room, new string[] { counts });
            if (counts.Length > 0)
            {
                Line(text, 308 - Measure(text, counts, 1), 18, counts, dimStyle, false);
            }
        }
        else if (live)
        {
            string label = boot != null ? boot.RoomLabel : "";
            int n = rows.Count;
            string players = n.ToString() + (n != 1 ? " PLAYERS" : " PLAYER");
            string head = Fits(room, new string[]
            {
                "ROOM " + label + "   " + players, "ROOM " + label + "  " + players, label + "  " + players, "ROOM " + label
            });
            if (head.Length > 0)
            {
                // RECOVERY: unsure — the line's height.
                Line(text, 308 - Measure(text, head, 1), 14, head, dimStyle, false);
            }
        }

        GillaBoardLook.Rule(px, 320, 240, 8, 311, 30);

        int count = entries.Count;
        int w = count <= 10 ? 304 : 296;
        int right = 8 + w - 6;
        int buildNow = GillaPhotonVersion.BuildCode;
        int y = 42;
        for (int i = 0; i < 10; i++, y += 18)
        {
            int index = i + top;
            bool has = index < count;
            if (has && picking.id != null && entries[index].id == picking.id)
            {
                Fill(8, y - 4, w, 16, GillaBoardLook.PickedBand);
            }
            else
            {
                Fill(8, y - 4, w, 16, (index & 1) == 0 ? GillaBoardLook.OtherBand : GillaBoardLook.Band);
            }
            if (!has)
            {
                continue;
            }
            Entry e = entries[index];
            float held = Held(i);
            if (held > 0f)
            {
                Fill(8, y - 4, Mathf.RoundToInt(w * held), 16, GillaBoardLook.PickedBand);
            }
            ScreenFont.Style nameStyle = new ScreenFont.Style
            {
                scale = 1,
                bold = e.you,
                colours = e.dim ? GillaBoardLook.Dim : (e.you ? GillaBoardLook.White : GillaBoardLook.Soft)
            };
            if (page == Page.Lobby)
            {
                string place = (index + 1).ToString();
                Line(text, 22 - Measure(text, place, 1), y, place,
                    new ScreenFont.Style { scale = 1, colours = index == 0 ? GillaBoardLook.White : GillaBoardLook.Dim }, false);
                Fill(26, y - 2, 12, 12, GillaBoardLook.Edge);
                Fill(27, y - 1, 10, 10, e.colour);
                string score = sandbox ? e.smashed.ToString() + " SMASHED" : "LV " + e.level.ToString();
                int sw = Measure(text, score, 1);
                Line(text, right - sw, y, score, nameStyle, false);
                int x = right - sw - 6;
                if (!string.IsNullOrEmpty(e.info))
                {
                    int iw = Measure(text, e.info, 1);
                    Line(text, x - iw, y, e.info, dimStyle, false);
                    x -= iw + 6;
                }
                // RECOVERY: unsure — a player on another build gets its number beside them ("V" + build) when
                // there's room for it, else nothing.
                if (e.build > 0 && buildNow > 0 && e.build != buildNow)
                {
                    string ver = "V" + e.build.ToString();
                    int vw = Measure(text, ver, 1);
                    if (x - 44 - vw >= Measure(text, "WWWW", 1))
                    {
                        Line(text, x - vw, y, ver, dimStyle, false);
                        x -= vw + 6;
                    }
                }
                Line(text, 44, y, Cut(e.name, x - 44), nameStyle, false);
            }
            else
            {
                int iw = string.IsNullOrEmpty(e.info) ? 0 : Measure(text, e.info, 1);
                if (iw > 0)
                {
                    Line(text, right - iw, y, e.info, dimStyle, false);
                }
                // RECOVERY: unsure — where the friends pages' names start.
                Line(text, 14, y, Cut(e.name, right - iw - 20), nameStyle, false);
            }
        }

        if (count > 10)
        {
            Fill(307, 38, 5, 178, GillaBoardLook.Band);
            int thumb = 1780 / count;
            if (thumb <= 8) thumb = 8;
            int span = count - 10;
            if (span <= 1) span = 1;
            Fill(307, (178 - thumb) * top / span + 38, 5, thumb, GillaBoardLook.Dots);
        }

        string foot;
        ScreenFont.Style footStyle = new ScreenFont.Style { scale = 1, colours = GillaBoardLook.White };
        if (picking.id != null)
        {
            if (chosen >= 0)
            {
                string voice = "";
                if (VoiceReason(chosen) && GillaVoiceReports.On)
                {
                    float secs = GillaVoiceRecall.Seconds(picking.uid);
                    if (secs > 0f)
                    {
                        voice = " (WITH " + Mathf.CeilToInt(Mathf.Min(secs, 30f)).ToString() + "S OF VOICE)";
                    }
                }
                // RECOVERY: unsure — the order of the countdown and the swap hint.
                foot = Reasons[chosen] + voice + " IN " + Mathf.Max(countdown, 0).ToString()
                    + (countdown >= 1 ? " - PRESS ANOTHER TO SWAP" : "");
            }
            else
            {
                foot = "WHY REPORT " + Cut(picking.name, 120) + "? KEYS BELOW";
            }
        }
        else if (friendsSays)
        {
            foot = friendsSaid;
        }
        else if (says)
        {
            foot = said;
        }
        else
        {
            footStyle = dimStyle;
            if (page != Page.Lobby)
            {
                if (!string.IsNullOrEmpty(GillaFriends.Problem)) foot = GillaFriends.Problem;
                else if (count == 0) foot = Empty();
                else if (page == Page.News) foot = "WHAT'S HAPPENED, NEWEST FIRST";
                else if (count > 10) foot = "ROLL THE WHEEL TO SEE EVERYONE";
                else foot = "HOLD A KEY DOWN TO USE IT";
            }
            else if (!live) foot = "NOT IN A ROOM";
            else if (count > 10) foot = "ROLL THE WHEEL TO SEE EVERYONE";
            // RECOVERY: unsure — which of the two the room's size picks.
            else foot = rows.Count > 1 ? "HOLD TO ADD / BLOCK" : "MUTE IS JUST FOR YOU. REPORTS COME TO US";
        }
        Line(text, 160, 224, foot, footStyle, true);

        tex.SetPixels32(px);
        tex.Apply(true);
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

    private string Empty()
    {
        switch (page)
        {
            case Page.Friends: return "NO FRIENDS YET: ADD SOMEONE ON THE LOBBY PAGE";
            // RECOVERY: unsure — the build looks these two up in a table; this is the order that reads right.
            case Page.Pending: return "NOBODY'S ASKED";
            case Page.Blocked: return "NOBODY'S BLOCKED";
            default: return "NOTHING YET";
        }
    }

    // The first of tries that fits in width, else the last cut to fit.
    public string Fits(int width, params string[] tries)
    {
        for (int i = 0; i < tries.Length; i++)
        {
            if (Measure(text, tries[i], 1) <= width)
            {
                return tries[i];
            }
        }
        return tries.Length == 0 ? "" : Cut(tries[tries.Length - 1], width);
    }

    private string Cut(string s, int width)
    {
        if (string.IsNullOrEmpty(s))
        {
            return "";
        }
        if (Measure(text, s, 1) <= width)
        {
            return s;
        }
        string t = s;
        while (t.Length >= 2 && Measure(text, t + "..", 1) > width)
        {
            t = t.Substring(0, t.Length - 1);
        }
        return t + "..";
    }

    private static int Measure(ScreenFont font, string s, int scale)
    {
        if (font != null)
        {
            return font.Measure(s, scale);
        }
        return PixelFont.Measure(s, scale);
    }

    private void Line(ScreenFont font, int x, int y, string line, ScreenFont.Style style, bool centred = true)
    {
        if (font != null)
        {
            if (centred)
            {
                font.DrawCentred(px, 320, 240, x, y, line, style);
            }
            else
            {
                font.Draw(px, 320, 240, x, y, line, style);
            }
            return;
        }
        int scale = style.scale > 1 ? style.scale : 1;
        if (centred)
        {
            x -= PixelFont.Measure(line, scale) / 2;
        }
        Color32 colour = style.colours != null && style.colours.Length > 0 ? style.colours[0] : GillaBoardLook.Solid;
        PixelFont.Draw(px, 320, 240, x, y, line, colour, scale);
    }

    private void Fill(int x, int y, int w, int h, Color32 colour)
    {
        PixelFont.Fill(px, 320, 240, x, y, w, h, colour);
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
}
